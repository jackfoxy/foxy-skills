/// Domain modeling with algebraic data types: a shopping cart system.
/// Demonstrates: discriminated unions, single-case wrapper types, records,
/// units of measure, Result-based error handling, and a result builder.
///   dotnet fsi 01-domain-modeling.fsx

/// FSharp.Core ships no `result { }` builder -- define the minimum we need.
type ResultBuilder() =
    member _.Return v = Ok v
    member _.ReturnFrom (r: Result<_, _>) = r
    member _.Bind (r, f) = Result.bind f r
    member _.Zero () = Ok ()
    member _.Delay f = f
    member _.Run f = f ()

let result = ResultBuilder()


[<Measure>] type USD
[<Measure>] type EUR

module Money =
    let usdToEur rate (amount : float<USD>) : float<EUR> = amount * rate / 1.0<USD> * 1.0<EUR>
    let eurToUsd rate (amount : float<EUR>) : float<USD> = amount / rate * 1.0<EUR> * 1.0<USD>

type CustomerId = CustomerId of string
type ProductId = ProductId of string
type Sku = Sku of string

type Product = {
    Id : ProductId
    Sku : Sku
    Name : string
    Price : float<USD>
}

type LineItem = {
    Product : Product
    Quantity : int
}

type ShippingAddress = {
    Street : string
    City : string
    State : string
    Zip : string
}

type PaymentMethod =
    | Card of brand: string * last4: string
    | BankTransfer of iban: string
    | Cryptocurrency of walletAddress: string

type CartError =
    | OutOfStock of ProductId
    | InvalidQuantity of int
    | NegativePrice
    | EmptyCart
    | PaymentFailed of reason: string

type Cart = {
    CustomerId : CustomerId
    Items : LineItem list
    Total : float<USD>
}

type Order = {
    Id : string
    CustomerId : CustomerId
    Items : LineItem list
    Total : float<USD>
    Tax : float<USD>
    Shipping : float<USD>
    Grand : float<USD>
    Address : ShippingAddress
    Payment : PaymentMethod
}

/// Validate and add item to cart
let addToCart (cart : Cart) (product : Product) (quantity : int) : Result<Cart, CartError> =
    if quantity <= 0 then
        Error (InvalidQuantity quantity)
    elif product.Price < 0.0<USD> then
        Error NegativePrice
    else
        let lineItem = { Product = product; Quantity = quantity }
        let newTotal = cart.Total + (product.Price * float quantity)
        Ok { cart with Items = lineItem :: cart.Items; Total = newTotal }

/// Calculate tax (8.5% default)
let calculateTax (subtotal : float<USD>) : float<USD> =
    subtotal * 0.085<USD> / 1.0<USD>

/// Create order from cart
let createOrder (cart : Cart) (address : ShippingAddress) (payment : PaymentMethod) : Result<Order, CartError> =
    if List.isEmpty cart.Items then
        Error EmptyCart
    else
        let tax = calculateTax cart.Total
        let shipping = 10.0<USD>  // Flat rate for demo
        let grand = cart.Total + tax + shipping

        Ok {
            Id = System.Guid.NewGuid().ToString()
            CustomerId = cart.CustomerId
            Items = cart.Items
            Total = cart.Total
            Tax = tax
            Shipping = shipping
            Grand = grand
            Address = address
            Payment = payment
        }

/// Pretty-print an order
let formatOrder (order : Order) : string =
    let (CustomerId custId) = order.CustomerId
    let itemLines =
        order.Items
        |> List.map (fun li ->
            sprintf
                "  %s x%d @ $%.2f = $%.2f"
                li.Product.Name
                li.Quantity
                (li.Product.Price / 1.0<USD>)
                (li.Product.Price * float li.Quantity / 1.0<USD>))
        |> String.concat "\n"

    sprintf "Order %s\nCustomer: %s\nItems:\n%s\n---\nSubtotal: $%.2f\nTax: $%.2f\nShipping: $%.2f\nTotal: $%.2f"
        order.Id
        custId
        itemLines
        (order.Total / 1.0<USD>)
        (order.Tax / 1.0<USD>)
        (order.Shipping / 1.0<USD>)
        (order.Grand / 1.0<USD>)

// Example usage
let demo () =
    let customerId = CustomerId "cust-123"
    let cart = { CustomerId = customerId; Items = []; Total = 0.0<USD> }

    let laptop = {
        Id = ProductId "prod-1"
        Sku = Sku "LAP-001"
        Name = "MacBook Pro"
        Price = 1299.99<USD>
    }

    let mouse = {
        Id = ProductId "prod-2"
        Sku = Sku "MOU-001"
        Name = "Magic Mouse"
        Price = 79.99<USD>
    }

    let outcome =
        result {
            let! cart1 = addToCart cart laptop 1
            let! cart2 = addToCart cart1 mouse 2

            let address = {
                Street = "123 Main St"
                City = "San Francisco"
                State = "CA"
                Zip = "94102"
            }

            let payment = Card ("Visa", "1234")

            let! order = createOrder cart2 address payment
            return formatOrder order
        }

    match outcome with
    | Ok summary -> printfn "%s" summary
    | Error err -> printfn "Error: %A" err

    // The error path, shown deliberately: quantity 0 is rejected by addToCart
    match addToCart cart laptop 0 with
    | Ok _ -> printfn "unexpected success"
    | Error err -> printfn "\nRejected as designed: %A" err

    // And an empty cart cannot become an order
    let emptyAddress = { Street = "x"; City = "y"; State = "z"; Zip = "0" }
    match createOrder cart emptyAddress (Card ("Visa", "0000")) with
    | Ok _ -> printfn "unexpected success"
    | Error err -> printfn "Rejected as designed: %A" err

demo ()
